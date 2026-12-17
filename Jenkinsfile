pipeline {
    agent any

    environment {
        PATH = "/usr/local/bin:/opt/homebrew/bin:/usr/bin:/bin:/usr/sbin:/sbin:${env.PATH}"
        IMAGE_TAG = "${env.BUILD_NUMBER}"
        DOCKER_IMAGE = "lab8-medserver:${IMAGE_TAG}"
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
                sh 'git log -1 --oneline'
            }
        }

        stage('Restore') {
            steps {
                sh 'dotnet restore Server/Server.csproj'
                sh 'dotnet restore Tests/Tests.csproj'
            }
        }

        stage('Build') {
            steps {
                sh 'dotnet build Server/Server.csproj --configuration Release --no-restore'
            }
        }

        stage('Test') {
            steps {
               sh 'dotnet test Tests/Tests.csproj --configuration Release --filter "FullyQualifiedName!~LoadTests"'
            }
        }

        stage('Package') {
            steps {
                sh 'docker build -t ${DOCKER_IMAGE} -f Server/Dockerfile .'
                sh 'docker images | grep lab8-medserver'
            }
        }

        stage('Deploy') {
            steps {
                sh 'kubectl set image deployment/medserver server=${DOCKER_IMAGE}'
                sh 'kubectl rollout status deployment/medserver --timeout=120s'
                sh 'kubectl get pods -l app=medserver'
            }
        }
    }

    post {
        success {
            echo "Pipeline SUCCESS. Image: ${DOCKER_IMAGE}"
        }
        failure {
            echo "Pipeline FAILED. Check logs."
        }
    }
}
